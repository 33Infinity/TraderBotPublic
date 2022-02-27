import Button from '@mui/material/Button';
import Grid from '@mui/material/Grid';
import Modal from "@material-ui/core/Modal";
import React, { useState } from 'react';
import { makeStyles } from "@material-ui/core/styles";
import { SingleSelect } from 'react-select-material-ui';

interface Props {
    modalOpen: boolean;
    closeModal: any;
    movingAveragePeriodOptions: string[];
    movingAverageColorOptions: string[];
    add: any;
}

function rand() {
    return Math.round(Math.random() * 20) - 10;
}

function getModalStyle() {
    const top = 50 + rand();
    const left = 50 + rand();

    return {
        top: `${top}%`,
        left: `${left}%`,
        transform: `translate(-${top}%, -${left}%)`
    };
}

const useStyles = makeStyles(theme => ({
    paper: {
        position: "absolute",
        width: 800,
        backgroundColor: theme.palette.background.paper,
        boxShadow: theme.shadows[5],
        padding: theme.spacing(4),
        outline: "none"
    }
}));

const MovingAverageModal: React.FC<Props> = (props: Props) => {
    const classes = useStyles();
    const [modalStyle] = useState(getModalStyle);
    const [movingAveragePeriodValue, setMovingAveragePeriodValue] = useState("");
    const [movingAverageColorValue, setMovingAverageColorValue] = useState("");

    const movingAveragePeriodValueChange = (value: string) => setMovingAveragePeriodValue(value);
    const movingAverageColorValueChange = (value: string) => setMovingAverageColorValue(value);

    const handleSave = () => {
        if (movingAveragePeriodValue === "" || movingAverageColorValue === "") {
            alert("Value cannot be empty");
            return;
        }
        props.add(movingAveragePeriodValue, movingAverageColorValue);
        props.closeModal();
    }
    
    return (
        <Modal
            aria-labelledby="Add Moving Average"
            open={props.modalOpen}
            onClose={() => props.closeModal}
        >
            <div style={modalStyle} className={classes.paper}>
                <Grid container>
                    <Grid xs={6}>
                        <SingleSelect placeholder="Select number of periods" value={movingAveragePeriodValue} options={props.movingAveragePeriodOptions} onChange={movingAveragePeriodValueChange} />
                    </Grid>
                    <Grid xs={2}>
                        <SingleSelect value={movingAverageColorValue} placeholder="Select color" options={props.movingAverageColorOptions} onChange={movingAverageColorValueChange} />
                    </Grid>
                    <Grid xs={2}>
                        <Button onClick={handleSave}>Save</Button>
                    </Grid>
                    <Grid xs={2}>
                        <Button onClick={() => props.closeModal()}>Cancel</Button>
                    </Grid>
                </Grid>
            </div>
        </Modal>
    );
}

export default MovingAverageModal;